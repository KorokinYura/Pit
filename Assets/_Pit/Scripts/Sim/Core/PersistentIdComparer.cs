using System.Collections.Generic;
using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Orders entities by PersistentId so per-location processing is deterministic.</summary>
    public struct PersistentIdComparer : IComparer<Entity>
    {
        private ComponentLookup<PersistentId> _persistentIds;

        public PersistentIdComparer(ComponentLookup<PersistentId> persistentIds)
        {
            _persistentIds = persistentIds;
        }

        public int Compare(Entity x, Entity y)
        {
            return _persistentIds[x].Value.CompareTo(_persistentIds[y].Value);
        }
    }
}
