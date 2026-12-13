using System.Collections.Generic;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// The stash's filled slots, in the stash's slot order, each with its slot index, and the entity that owns the stash.
    /// <see cref="StashReader"/> fills it in place.
    /// </summary>
    public sealed class StashSnapshot
    {
        private readonly List<SlotItem> _items = new List<SlotItem>();
        private readonly List<int> _slots = new List<int>();

        /// <summary>The stash's entity; <see cref="Entity.Null"/> before there is a stash.</summary>
        public Entity Owner { get; private set; }

        /// <summary>The filled slots' items, in slot order.</summary>
        public IReadOnlyList<SlotItem> Items => _items;

        /// <summary>The stash slot of each of <see cref="Items"/>, ascending.</summary>
        public IReadOnlyList<int> Slots => _slots;

        public int Count => _items.Count;

        /// <summary>What a stash slot holds; empty for an empty slot or one past the stash's end.</summary>
        public SlotItem Find(int slot)
        {
            int index = IndexOf(slot);
            return index >= 0 ? _items[index] : default;
        }

        /// <summary>Where a stash slot is in <see cref="Items"/>; -1 for an empty one.</summary>
        public int IndexOf(int slot)
        {
            int low = 0;
            int high = _slots.Count - 1;
            while (low <= high)
            {
                int middle = (low + high) >> 1;
                int found = _slots[middle];
                if (found == slot)
                {
                    return middle;
                }

                if (found < slot)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return -1;
        }

        /// <summary>Returns whether anything differs from before, as the other setters do.</summary>
        internal bool SetOwner(Entity owner)
        {
            bool isChanged = owner != Owner;
            Owner = owner;
            return isChanged;
        }

        /// <summary>The filled slot at an index of <see cref="Items"/>.</summary>
        internal bool Set(int index, int slot, in SlotItem item)
        {
            if (index == _items.Count)
            {
                _items.Add(item);
                _slots.Add(slot);
                return true;
            }

            if (_slots[index] == slot && _items[index].Equals(item))
            {
                return false;
            }

            _items[index] = item;
            _slots[index] = slot;
            return true;
        }

        /// <summary>How many filled slots there are.</summary>
        internal bool EndAt(int count)
        {
            if (_items.Count <= count)
            {
                return false;
            }

            _items.RemoveRange(count, _items.Count - count);
            _slots.RemoveRange(count, _slots.Count - count);
            return true;
        }
    }
}
