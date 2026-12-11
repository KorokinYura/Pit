using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// How many of an item the stash has: read-only, at each question, with no allocation. Ask only for a character in
    /// the hub, the only place the stash is used from.
    /// </summary>
    public sealed class StashCounts
    {
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _stash;
        private readonly EntityQuery _content;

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

            return new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(stash, true), content.Blob).CountOf(item);
        }
    }
}
