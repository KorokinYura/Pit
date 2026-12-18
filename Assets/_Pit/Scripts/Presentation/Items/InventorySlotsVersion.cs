using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Presentation.Items
{
    /// <summary>
    /// Whether an inventory's slots may have changed (a character's bag, the stash), for reads that skip an unchanged one:
    /// its slots' chunk change version. A write outside the systems in the world's current version keeps that version, so
    /// what was read at it may miss a later write (<see cref="IsCurrent"/>).
    /// </summary>
    public sealed class InventorySlotsVersion
    {
        private readonly EntityManager _entityManager;

        public InventorySlotsVersion(EntityManager entityManager)
        {
            _entityManager = entityManager;
        }

        /// <summary>The version now of the slots of an entity that has some.</summary>
        public uint Read(Entity owner)
        {
            // A job's write moves the version when the job has run.
            _entityManager.CompleteDependencyBeforeRO<InventorySlot>();
            var slots = _entityManager.GetBufferTypeHandle<InventorySlot>(true);
            return _entityManager.GetChunk(owner).GetChangeVersion(ref slots);
        }

        /// <summary>Whether a version is the world's current one, which a later write outside the systems keeps.</summary>
        public bool IsCurrent(uint version)
        {
            return version == _entityManager.GlobalSystemVersion;
        }
    }
}
