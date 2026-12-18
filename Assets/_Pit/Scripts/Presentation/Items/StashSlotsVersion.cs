using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// The one check of whether the stash's slots may have changed, for the stash's reads: the stash entity and its slots'
    /// version (<see cref="InventorySlotsVersion"/>).
    /// </summary>
    public sealed class StashSlotsVersion
    {
        private readonly InventorySlotsVersion _slots;
        private readonly EntityQuery _stash;

        public StashSlotsVersion(EntityManager entityManager)
        {
            _slots = new InventorySlotsVersion(entityManager);
            // Owned by the world and disposed with it.
            _stash = entityManager.CreateEntityQuery(ComponentType.ReadOnly<SharedStash>(), ComponentType.ReadOnly<InventorySlot>());
        }

        /// <summary>The stash entity; Entity.Null before there is a stash.</summary>
        public Entity Find()
        {
            _stash.TryGetSingletonEntity<SharedStash>(out var stash);
            return stash;
        }

        /// <summary>The stash and its slots' change version now; false before there is a stash.</summary>
        public bool TryRead(out Entity stash, out uint version)
        {
            version = 0;
            if (!_stash.TryGetSingletonEntity<SharedStash>(out stash))
            {
                return false;
            }

            version = _slots.Read(stash);
            return true;
        }

        /// <summary>Whether a version is the world's current one, which a later write outside the systems keeps.</summary>
        public bool IsCurrent(uint version)
        {
            return _slots.IsCurrent(version);
        }
    }
}
