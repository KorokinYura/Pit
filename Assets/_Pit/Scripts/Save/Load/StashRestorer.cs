using System.Collections.Generic;
using System.Linq;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>Restores the shared stash, with the items that lost their place elsewhere, and the recent sales.</summary>
    internal sealed class StashRestorer
    {
        /// <summary>A stash slot index at or above this is corrupt: its item goes to the first free stash slot instead.</summary>
        private const int MaxStashSlot = 100_000;

        private readonly LoadContext _context;
        private readonly EntityCommandBuffer _commands;
        private readonly BlobAssetReference<ContentBlob> _content;

        public StashRestorer(LoadContext context)
        {
            _context = context;
            _commands = context.Commands;
            _content = context.Content;
        }

        public void RestoreStash(List<ItemSlotRecord> records)
        {
            var stash = _commands.SetBuffer<InventorySlot>(_context.GetSingletonEntity<SharedStash>());
            int size = records.Where(slot => slot != null && slot.Slot >= 0 && slot.Slot < MaxStashSlot).Select(slot => slot.Slot + 1).DefaultIfEmpty(0).Max();
            stash.Resize(size, NativeArrayOptions.ClearMemory);
            foreach (var slot in records)
            {
                string place = $"Stash slot {slot?.Slot}";
                if (!_context.TryReadStack(slot, place, out var stack))
                {
                    continue;
                }

                if (slot!.Slot < 0 || slot.Slot >= size || !stash[slot.Slot].IsEmpty)
                {
                    _context.MoveToStash(stack, $"{place} is out of range or taken");
                    continue;
                }

                stash[slot.Slot] = new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
            }

            foreach (var stack in _context.ToStash)
            {
                PlaceInStash(stash, stack);
            }

            while (stash.Length > 0 && stash[stash.Length - 1].IsEmpty)
            {
                stash.RemoveAt(stash.Length - 1);
            }
        }

        private void PlaceInStash(DynamicBuffer<InventorySlot> stash, ItemStack stack)
        {
            var slot = new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
            for (int i = 0; i < stash.Length; i++)
            {
                if (stash[i].IsEmpty)
                {
                    stash[i] = slot;
                    return;
                }
            }

            stash.Add(slot);
        }

        public void RestoreBuyback(List<BuybackRecord> records)
        {
            int capacity = _context.GetSingleton<EconomyRules>().BuybackCapacity;
            var valid = records.Where(entry => entry != null && entry.Count > 0 && entry.Price >= 0 && _content.Value.FindItem(new ContentId(entry.ItemId)) >= 0).ToList();
            if (valid.Count != records.Count)
            {
                _context.Warn($"{records.Count - valid.Count} recent sales hold an unknown item or invalid numbers; they can't be bought back.");
            }

            if (valid.Count > capacity)
            {
                _context.Warn($"Only the last {capacity} of {valid.Count} recent sales are kept.");
                valid = valid.Skip(valid.Count - capacity).ToList();
            }

            // Sale ids aren't saved; the restored entries continue this world's counter, so an id seen before the
            // load can never name one of them.
            var list = _context.GetSingletonEntity<BuybackList>();
            var buyback = _commands.SetBuffer<BuybackEntry>(list);
            ulong saleId = _context.GetSingleton<BuybackList>().LastSaleId;
            foreach (var entry in valid)
            {
                var itemId = new ContentId(entry.ItemId);
                int maxStack = _content.Value.Items[_content.Value.FindItem(itemId)].MaxStack;
                int count = entry.Count;
                long price = entry.Price;
                if (count > maxStack)
                {
                    _context.Warn($"A recent sale holds {count} items, but a stack now takes {maxStack}; only {maxStack} can be bought back, for their share of the price.");
                    price = entry.Price / count * maxStack + entry.Price % count * maxStack / count;
                    count = maxStack;
                }

                var instance = _context.ResolveInstance(entry.InstanceId, itemId, "A recent sale");
                buyback.Add(new BuybackEntry { SaleId = ++saleId, ItemId = itemId, Count = count, Instance = instance, Price = price });
            }

            _commands.SetComponent(list, new BuybackList { LastSaleId = saleId });
        }
    }
}
