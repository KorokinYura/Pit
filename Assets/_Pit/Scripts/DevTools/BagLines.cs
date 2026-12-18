using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// A character's bag as the Debug window lists it (decision 78): a line for each filled slot, in the slots' order. One
    /// opening's: read-only, the slots read again only when they may have changed (<see cref="InventorySlotsVersion"/>), a
    /// line written again only when its slot did.
    /// </summary>
    public sealed class BagLines
    {
        private const string LockedWord = " (locked)";

        private readonly EntityManager _entityManager;
        private readonly ContentAssetIndex _assets;
        private readonly InventorySlotsVersion _slots;
        // What each line says, by its place.
        private readonly List<(ContentId Item, int Count, bool IsLocked)> _items = new List<(ContentId Item, int Count, bool IsLocked)>();
        private readonly List<string> _lines = new List<string>();
        private Entity _owner;
        private uint _readAt;
        // A read made at the world's current version may miss a later write in that same version.
        private bool _isSure;

        public BagLines(World world, ContentAssetIndex assets)
        {
            _entityManager = world.EntityManager;
            _assets = assets;
            _slots = new InventorySlotsVersion(_entityManager);
        }

        public IReadOnlyList<string> Lines => _lines;

        /// <summary>Grows when the lines change.</summary>
        public uint Version { get; private set; }

        /// <summary>Reads a character's bag if it may have changed since the last read; Entity.Null for nobody's, no lines.</summary>
        public void Read(Entity owner)
        {
            if (owner == Entity.Null)
            {
                _owner = owner;
                EndAt(0);
                return;
            }

            uint version = _slots.Read(owner);
            if (_isSure && owner == _owner && version == _readAt)
            {
                return;
            }

            _owner = owner;
            _readAt = version;
            _isSure = !_slots.IsCurrent(version);
            Fill(_entityManager.GetBuffer<InventorySlot>(owner, true));
        }

        private void Fill(DynamicBuffer<InventorySlot> slots)
        {
            int count = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (!slot.IsEmpty)
                {
                    Set(count++, (slot.ItemId, slot.Count, slot.IsLocked));
                }
            }

            EndAt(count);
        }

        private void Set(int place, (ContentId Item, int Count, bool IsLocked) item)
        {
            if (place < _items.Count && _items[place] == item)
            {
                return;
            }

            string line = $"{_assets.ItemName(item.Item)} \u00d7{item.Count}{(item.IsLocked ? LockedWord : "")}";
            if (place < _items.Count)
            {
                _items[place] = item;
                _lines[place] = line;
            }
            else
            {
                _items.Add(item);
                _lines.Add(line);
            }

            Version++;
        }

        /// <summary>No line from a place on.</summary>
        private void EndAt(int count)
        {
            if (count < _items.Count)
            {
                _items.RemoveRange(count, _items.Count - count);
                _lines.RemoveRange(count, _lines.Count - count);
                Version++;
            }
        }
    }
}
