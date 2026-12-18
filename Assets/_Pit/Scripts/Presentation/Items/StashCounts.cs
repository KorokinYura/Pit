using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// How many of an item the stash has, and what room taking some leaves (for the craft rule): read-only, with no
    /// allocation once warm. An item's stacks are read again only after the stash may have changed (its slots' change version
    /// moved); what is asked of them then reads only them. Ask only for a character in the hub, the only place the stash is
    /// used from.
    /// </summary>
    public sealed class StashCounts : IItemCounts
    {
        private readonly EntityManager _entityManager;
        private readonly StashSlotsVersion _slots;
        private readonly EntityQuery _content;
        private readonly Dictionary<ContentId, ItemStacks> _items = new Dictionary<ContentId, ItemStacks>();
        // The counts of each read item's plain stacks, item after item, its last slot first, as they are taken from.
        private readonly List<int> _stackCounts = new List<int>();
        // How many slots hold something; -1 before it is counted.
        private int _filled = -1;
        // What the counts were made from.
        private Entity _countedStash;
        private BlobAssetReference<ContentBlob> _countedContent;
        private uint _countedVersion;
        // Whether the counts were made in the world's current version, which a later write outside the systems keeps.
        private bool _isCountedCurrent;
        private uint _version;

        public StashCounts(World world)
        {
            _entityManager = world.EntityManager;
            // Owned by the world and disposed with it.
            _slots = new StashSlotsVersion(_entityManager);
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        /// <summary>
        /// Moves each time the counts are made again (the stash or the content may have changed), so a reader of several
        /// counts makes what it made from them again only then; 0 before there is a stash. Reading it checks the stash, so
        /// it may forget the counts and move itself.
        /// </summary>
        public uint Version
        {
            get
            {
                TryCheck(out _, out _);
                return _version;
            }
        }

        int IItemCounts.CountOf(ContentId item) => Of(item);

        /// <summary>Counts as the rules that take an item do; 0 before there is a stash.</summary>
        public int Of(ContentId item)
        {
            return TryCheck(out var stash, out _) ? StacksOf(item, stash).Count : 0;
        }

        /// <summary>As <see cref="InventoryEditor.CountEmptied"/>; 0 before there is a stash.</summary>
        public int CountEmptied(ContentId item, int count)
        {
            if (!TryCheck(out var stash, out _))
            {
                return 0;
            }

            var stacks = StacksOf(item, stash);
            int emptied = 0;
            while (emptied < stacks.Length && _stackCounts[stacks.First + emptied] <= count)
            {
                count -= _stackCounts[stacks.First + emptied];
                emptied++;
            }

            return emptied;
        }

        /// <summary>As the stash's <see cref="InventoryEditor.CalculateCapacity"/>; 0 before there is a stash.</summary>
        public int CalculateCapacity(ContentId item, int freedSlots, int takenCount)
        {
            if (!TryCheck(out var stash, out var content))
            {
                return 0;
            }

            int index = content.Value.FindItem(item);
            if (index < 0)
            {
                return 0;
            }

            int maxStack = content.Value.Items[index].MaxStack;
            var stacks = StacksOf(item, stash);
            long room = 0;
            for (int i = stacks.First; i < stacks.First + stacks.Length; i++)
            {
                int taken = Math.Min(takenCount, _stackCounts[i]);
                takenCount -= taken;
                room += _stackCounts[i] > taken ? Math.Max(0, maxStack - _stackCounts[i] + taken) : 0;
            }

            if (_filled < 0)
            {
                _filled = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(stash, true), content).CountFilled();
            }

            int free = Math.Max(0, _entityManager.GetComponentData<SharedStash>(stash).Capacity - _filled);
            return (int)Math.Min(((long)free + freedSlots) * maxStack + room, int.MaxValue);
        }

        /// <summary>The item's plain stacks, read once until the stash may have changed.</summary>
        private ItemStacks StacksOf(ContentId item, Entity stash)
        {
            if (_items.TryGetValue(item, out var stacks))
            {
                return stacks;
            }

            stacks.First = _stackCounts.Count;
            var slots = _entityManager.GetBuffer<InventorySlot>(stash, true).AsNativeArray();
            for (int i = slots.Length - 1; i >= 0; i--)
            {
                var slot = slots[i];
                if (slot.ItemId == item && slot.Instance == Entity.Null)
                {
                    _stackCounts.Add(slot.Count);
                    stacks.Count += slot.Count;
                }
            }

            stacks.Length = _stackCounts.Count - stacks.First;
            _items.Add(item, stacks);
            return stacks;
        }

        /// <summary>The stash and the content, the counts forgotten when they may have changed; false before there is a stash.</summary>
        private bool TryCheck(out Entity stash, out BlobAssetReference<ContentBlob> content)
        {
            content = default;
            if (!_content.TryGetSingleton<ContentDatabase>(out var database) || !_slots.TryRead(out stash, out uint version))
            {
                stash = Entity.Null;
                return false;
            }

            content = database.Blob;
            // A later write in the world's current version keeps that version, so a count made at it is never kept: not while
            // the version is current, nor at the first check after it stopped being current.
            bool isCurrent = _slots.IsCurrent(version);
            if (stash != _countedStash || content != _countedContent || version != _countedVersion || isCurrent || _isCountedCurrent)
            {
                _items.Clear();
                _stackCounts.Clear();
                _filled = -1;
                _countedStash = stash;
                _countedContent = content;
                _countedVersion = version;
                _version++;
            }

            _isCountedCurrent = isCurrent;

            return true;
        }

        /// <summary>An item's plain stacks: how many of it they hold, and where their counts are.</summary>
        private struct ItemStacks
        {
            public int Count;
            public int First;
            public int Length;
        }
    }
}
