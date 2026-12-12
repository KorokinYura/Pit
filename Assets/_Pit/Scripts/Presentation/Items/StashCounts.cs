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
    public sealed class StashCounts
    {
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _stash;
        private readonly EntityQuery _content;
        // What the counts were made from.
        private readonly Dictionary<ContentId, int> _counts = new Dictionary<ContentId, int>();
        private Entity _countedStash;
        private BlobAssetReference<ContentBlob> _countedContent;
        private uint _countedVersion;

        public StashCounts(World world)
        {
            _entityManager = world.EntityManager;
            // Owned by the world and disposed with it.
            _stash = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SharedStash>(), ComponentType.ReadOnly<InventorySlot>());
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        /// <summary>Counts as the rules that take an item do; 0 before there is a stash.</summary>
        public int Of(ContentId item)
        {
            if (!_stash.TryGetSingletonEntity<SharedStash>(out var stash) || !_content.TryGetSingleton<ContentDatabase>(out var content))
            {
                return 0;
            }

            // A job's write moves the version when the job has run.
            _entityManager.CompleteDependencyBeforeRO<InventorySlot>();
            var slots = _entityManager.GetBufferTypeHandle<InventorySlot>(true);
            uint version = _entityManager.GetChunk(stash).GetChangeVersion(ref slots);
            // A later write in the world's current version keeps that version, so a count made at it is never kept.
            if (stash != _countedStash || content.Blob != _countedContent || version != _countedVersion || version == _entityManager.GlobalSystemVersion)
            {
                _counts.Clear();
                _countedStash = stash;
                _countedContent = content.Blob;
                _countedVersion = version;
            }

            if (!_counts.TryGetValue(item, out int count))
            {
                count = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(stash, true), content.Blob).CountOf(item);
                _counts.Add(item, count);
            }

            return count;
        }
    }
}
