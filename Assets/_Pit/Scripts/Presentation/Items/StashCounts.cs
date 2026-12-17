using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// How many of an item the stash has: read-only, with no allocation once warm. An item is counted again only after the
    /// stash may have changed (its slots' change version moved). Ask only for a character in the hub, the only place the
    /// stash is used from.
    /// </summary>
    public sealed class StashCounts : IItemCounts
    {
        private readonly EntityManager _entityManager;
        private readonly StashSlotsVersion _slots;
        private readonly EntityQuery _content;
        // What the counts were made from.
        private readonly Dictionary<ContentId, int> _counts = new Dictionary<ContentId, int>();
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
            if (!TryCheck(out var stash, out var content))
            {
                return 0;
            }

            if (!_counts.TryGetValue(item, out int count))
            {
                count = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(stash, true), content).CountOf(item);
                _counts.Add(item, count);
            }

            return count;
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
                _counts.Clear();
                _countedStash = stash;
                _countedContent = content;
                _countedVersion = version;
                _version++;
            }

            _isCountedCurrent = isCurrent;

            return true;
        }
    }
}
