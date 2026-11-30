using Pit.Core.Content;

namespace Pit.Core.Items
{
    public sealed class Container
    {
        private readonly ItemStack?[] _slots;

        public Container(int slotCount) { _slots = new ItemStack?[slotCount]; }

        public int SlotCount => _slots.Length;

        public ItemStack? this[int slot] => _slots[slot];

        /// <summary>Returns how many items were actually placed.</summary>
        public int TryAdd(ItemDef def, int count)
        {
            int remaining = count;
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                var s = _slots[i];
                if (s == null || s.ItemId != def.Id) continue;
                int add = System.Math.Min(remaining, def.MaxStack - s.Count);
                if (add <= 0) continue;
                s.Count += add;
                remaining -= add;
            }
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (_slots[i] != null) continue;
                int add = System.Math.Min(remaining, def.MaxStack);
                if (add <= 0) break;
                _slots[i] = new ItemStack(def.Id, add);
                remaining -= add;
            }
            return count - remaining;
        }

        public bool CanAcceptAny(ItemDef def)
        {
            foreach (var s in _slots)
            {
                if (s == null) return true;
                if (s.ItemId == def.Id && s.Count < def.MaxStack) return true;
            }
            return false;
        }

        public int CountOf(string itemId)
        {
            int total = 0;
            foreach (var s in _slots)
                if (s != null && s.ItemId == itemId) total += s.Count;
            return total;
        }
    }
}
