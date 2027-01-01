using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// All a character has on it, the bag's items and then the worn ones, moved into the stash as a whole: ask
    /// <see cref="Fit"/> first, which changes nothing, then <see cref="PlaceIn"/>.
    /// </summary>
    public readonly struct CarriedItems
    {
        private readonly DynamicBuffer<InventorySlot> _bag;
        private readonly DynamicBuffer<EquipmentSlot> _worn;
        private readonly BlobAssetReference<ContentBlob> _content;

        public CarriedItems(DynamicBuffer<InventorySlot> bag, DynamicBuffer<EquipmentSlot> worn, BlobAssetReference<ContentBlob> content)
        {
            _bag = bag;
            _worn = worn;
            _content = content;
        }

        private int Length => _bag.Length + _worn.Length;

        /// <summary>Whether all of it has room there together; never with an item missing from content, which has no place anywhere.</summary>
        public bool Fit(InventoryEditor stash)
        {
            // As if no stack there had room: enough for all but a nearly full stash, and it reads each item once.
            long most = 0;
            for (int i = 0; i < Length; i++)
            {
                var stack = StackAt(i);
                if (stack.IsEmpty)
                {
                    continue;
                }

                int maxStack = MaxStackOf(stack.ItemId);
                if (maxStack <= 0 || (!IsPlain(stack, maxStack) && stack.Count > maxStack))
                {
                    return false;
                }

                most += SlotsFor(stack.Count, maxStack);
            }

            int free = stash.CountFree();
            return most <= free || CountSlots(stash) <= free;
        }

        /// <summary>Puts all of it there, after <see cref="Fit"/>: each item keeps its instance, and a locked one stays locked, with the stack it tops up.</summary>
        public void PlaceIn(InventoryEditor stash)
        {
            for (int i = 0; i < Length; i++)
            {
                var stack = StackAt(i);
                if (stack.IsEmpty)
                {
                    continue;
                }

                if (stack.IsLocked && IsPlain(stack, MaxStackOf(stack.ItemId)))
                {
                    stash.TryAddLocked(stack.ItemId, stack.Count);
                }
                else
                {
                    stash.TryPlace(stack);
                }
            }
        }

        /// <summary>How many empty slots all of it takes, once the stacks there are topped up.</summary>
        private long CountSlots(InventoryEditor stash)
        {
            long slots = 0;
            for (int i = 0; i < Length; i++)
            {
                var stack = StackAt(i);
                if (stack.IsEmpty)
                {
                    continue;
                }

                int maxStack = MaxStackOf(stack.ItemId);
                if (!IsPlain(stack, maxStack))
                {
                    slots++;
                }
                else if (IsFirstPlain(i, stack.ItemId))
                {
                    slots += SlotsFor(CountPlain(stack.ItemId) - stash.CountRoomInStacks(stack.ItemId), maxStack);
                }
            }

            return slots;
        }

        private ItemStack StackAt(int place)
        {
            if (place < _bag.Length)
            {
                var held = _bag[place];
                return new ItemStack { ItemId = held.ItemId, Count = held.Count, Instance = held.Instance, IsLocked = held.IsLocked };
            }

            var worn = _worn[place - _bag.Length];
            return new ItemStack { ItemId = worn.ItemId, Count = 1, Instance = worn.Instance, IsLocked = worn.IsLocked };
        }

        private bool IsFirstPlain(int place, ContentId itemId)
        {
            for (int i = 0; i < place; i++)
            {
                var stack = StackAt(i);
                if (stack.ItemId == itemId && stack.Instance == Entity.Null)
                {
                    return false;
                }
            }

            return true;
        }

        private long CountPlain(ContentId itemId)
        {
            long count = 0;
            for (int i = 0; i < Length; i++)
            {
                var stack = StackAt(i);
                count += stack.ItemId == itemId && stack.Instance == Entity.Null ? stack.Count : 0;
            }

            return count;
        }

        /// <summary>Whether it goes into stacks of its item; an upgraded or a single item takes a slot of its own.</summary>
        private bool IsPlain(in ItemStack stack, int maxStack)
        {
            return stack.Instance == Entity.Null && maxStack > 1;
        }

        private long SlotsFor(long count, int maxStack)
        {
            return count > 0 ? (count + maxStack - 1) / maxStack : 0;
        }

        private int MaxStackOf(ContentId itemId)
        {
            int index = _content.Value.FindItem(itemId);
            return index < 0 ? 0 : _content.Value.Items[index].MaxStack;
        }
    }
}
