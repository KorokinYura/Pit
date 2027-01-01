using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Adds, places and removes items in a slot inventory. Stackable items top up existing stacks first (ascending slot
    /// order, up to MaxStack), then fill empty slots in ascending order; a full inventory still tops up stacks. A
    /// growing inventory (the shared stash) appends slots when the existing ones are full, up to its limit of filled
    /// slots, and trims trailing empty slots after removing, so filled slots never move. The limit is its capacity, or
    /// what it already holds when that is more, taken when the editor is made: make one per operation, before the
    /// operation removes anything, so the slots it frees count as room also over the capacity.
    /// The forge's StashCounts mirrors the order TryRemove takes in and the room (CountEmptied, CalculateCapacity): change
    /// both together; CraftRoomTests holds them to each other.
    /// </summary>
    public struct InventoryEditor : IItemCounts
    {
        private DynamicBuffer<InventorySlot> _slots;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly bool _isGrowing;
        private readonly int _filledLimit;

        /// <summary>An inventory with exactly the slots it has.</summary>
        public InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content)
        {
            _slots = slots;
            _content = content;
            _isGrowing = false;
            _filledLimit = 0;
        }

        /// <summary>A growing inventory that may hold this many filled slots, or as many as it holds now when that is more.</summary>
        public InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content, int growthCapacity)
            : this(slots, content)
        {
            _isGrowing = true;
            _filledLimit = math.max(growthCapacity, CountFilled());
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

        /// <summary>Adds up to <paramref name="count"/> locked items: a stack it tops up becomes locked too. Returns how many were added.</summary>
        public int TryAddLocked(ContentId itemId, int count)
        {
            return Add(itemId, count, true, true);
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

            if (_isGrowing)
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
        /// How many more of the item fit: free room in its stacks plus MaxStack per free slot, counting
        /// <paramref name="freedSlots"/> slots that are emptied first; 0 for an item missing from content. When some of the
        /// item itself are taken first (<paramref name="takenCount"/>, as TryRemove takes them), the room they leave in a
        /// stack counts, and the slots they empty must be among the freed ones.
        /// </summary>
        public int CalculateCapacity(ContentId itemId, int freedSlots = 0, int takenCount = 0)
        {
            int maxStack = MaxStackOf(itemId);
            if (maxStack <= 0)
            {
                return 0;
            }

            int filled = 0;
            long stackRoom = 0;
            for (int i = _slots.Length - 1; i >= 0; i--)
            {
                var slot = _slots[i];
                if (slot.IsEmpty)
                {
                    continue;
                }

                filled++;
                if (slot.ItemId == itemId && slot.Instance == Entity.Null)
                {
                    int taken = math.min(takenCount, slot.Count);
                    takenCount -= taken;
                    stackRoom += slot.Count > taken ? math.max(0, maxStack - slot.Count + taken) : 0;
                }
            }

            long freeSlots = (long)CalculateFree(filled) + freedSlots;
            return (int)math.min(freeSlots * maxStack + stackRoom, int.MaxValue);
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

        /// <summary>How many slots TryRemove would empty, taking this many of the item; reads no content.</summary>
        public int CountEmptied(ContentId itemId, int count)
        {
            int emptied = 0;
            for (int i = _slots.Length - 1; i >= 0 && count > 0; i--)
            {
                var slot = _slots[i];
                if (slot.ItemId != itemId || slot.Instance != Entity.Null)
                {
                    continue;
                }

                emptied += slot.Count <= count ? 1 : 0;
                count -= slot.Count;
            }

            return emptied;
        }

        /// <summary>How many more slots may be filled: the empty ones and, for a growing inventory, those it may still append; reads no content.</summary>
        public int CountFree()
        {
            return CalculateFree(CountFilled());
        }

        /// <summary>How many more of the item its plain stacks take; 0 for an item missing from content.</summary>
        public long CountRoomInStacks(ContentId itemId)
        {
            int maxStack = MaxStackOf(itemId);
            long room = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].ItemId == itemId && _slots[i].Instance == Entity.Null)
                {
                    room += math.max(0, maxStack - _slots[i].Count);
                }
            }

            return room;
        }

        /// <summary>How many slots hold something; reads no content.</summary>
        public int CountFilled()
        {
            int filled = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].IsEmpty)
                {
                    filled++;
                }
            }

            return filled;
        }

        private int Add(ContentId itemId, int count, bool isLocked, bool isLockingStacks = false)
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
                slot.IsLocked |= isLockingStacks;
                _slots[i] = slot;
                remaining -= added;
            }

            int free = remaining > 0 ? CalculateFree(CountFilled()) : 0;
            for (int i = 0; i < _slots.Length && remaining > 0 && free > 0; i++)
            {
                if (!_slots[i].IsEmpty)
                {
                    continue;
                }

                int added = math.min(remaining, maxStack);
                _slots[i] = new InventorySlot { ItemId = itemId, Count = added, IsLocked = isLocked };
                remaining -= added;
                free--;
            }

            // Only a growing inventory still has free slots here: a bag's were all just filled.
            for (; remaining > 0 && free > 0; free--)
            {
                int added = math.min(remaining, maxStack);
                _slots.Add(new InventorySlot { ItemId = itemId, Count = added, IsLocked = isLocked });
                remaining -= added;
            }

            return count - remaining;
        }

        /// <summary>With this many filled, how many more slots may be: empty ones and, for a growing inventory, ones it may still append.</summary>
        private int CalculateFree(int filled)
        {
            return math.max(0, (_isGrowing ? _filledLimit : _slots.Length) - filled);
        }

        /// <summary>The first empty slot, a new one when a growing inventory has none, or -1 when no more may be filled.</summary>
        private int FindEmptySlot()
        {
            if (CalculateFree(CountFilled()) == 0)
            {
                return -1;
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].IsEmpty)
                {
                    return i;
                }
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
